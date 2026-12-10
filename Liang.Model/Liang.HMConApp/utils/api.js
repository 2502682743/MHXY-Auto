 const BASE_URL = 'http://127.0.0.1:5556';
//const BASE_URL = 'http://localhost:5556';

// 访问令牌由登录接口签发，所有接口请求都需要携带
const getToken = () => uni.getStorageSync('authToken') || '';

const 处理未授权 = () => {
	uni.removeStorageSync('authToken');
	uni.removeStorageSync('tokenExpireAt');
	uni.showToast({ title: '登录已过期，请重新登录', icon: 'none' });
	setTimeout(() => {
		uni.reLaunch({ url: '/pages/login/index' });
	}, 800);
};

const request = (options) => {
	return new Promise((resolve, reject) => {
		const token = getToken();
		const header = {
			'Content-Type': 'application/json',
			...options.header
		};
		if (token) {
			header['Authorization'] = 'Bearer ' + token;
		}

		uni.request({
			url: BASE_URL + (options.url || ''),
			method: options.method || 'GET',
			data: options.data || {},
			header: header,
			success: (res) => {
				if (res.statusCode === 200 || res.statusCode === 201) {
					resolve(res.data);
				} else if (res.statusCode === 401) {
					处理未授权();
					reject(res);
				} else {
					reject(res);
				}
			},
			fail: (err) => {
				reject(err);
			}
		});
	});
};

const api = {
	// 用户相关
	getUsers: (email) => {
		let url = "/api/GetUsers";
		if (email) {
			url += `?email=${encodeURIComponent(email)}`;
		}
		return request({
			url
		});
	},
	login: (email, password) => request({
		url: "/api/Login",
		method: "POST",
		data: {
			Email: email,
			Password: password
		}
	}),
	createUser: (user) => request({
		url: "/api/CreateUser",
		method: "POST",
		data: user
	}),
	createUserClient: (requestData) => request({
		url: "/api/CreateUserClient",
		method: "POST",
		data: requestData
	}),

	// 客户端相关
	getClients: (userId, clientId) => {
		if (!userId) {
			return Promise.reject(new Error('UserId is required'));
		}
		let url = `/api/GetClients?userId=${userId}`;
		if (clientId) {
			url += `&clientId=${encodeURIComponent(clientId)}`;
		}
		return request({
			url
		});
	},
	createClient: (client) => request({
		url: "/api/CreateClient",
		method: "POST",
		data: client
	}),
	deleteClient: (userId, clientId) => request({
		url: `/api/DeleteClient?userId=${userId}&clientId=${clientId}`,
		method: "DELETE"
	}),

	// 客户端状态相关
	getClientStatuses: (userId, clientId) => {
		if (!userId) {
			return Promise.reject(new Error('UserId is required'));
		}
		let url = `/api/GetClientStatuses?userId=${userId}`;
		if (clientId) {
			url += `&clientId=${encodeURIComponent(clientId)}`;
		}
		return request({
			url
		});
	},
	createClientStatus: (clientStatus) => request({
		url: "/api/CreateClientStatus",
		method: "POST",
		data: clientStatus
	}),

	// 客户端截图相关
	getClientScreenshot: async (clientId) => {
		return new Promise((resolve, reject) => {
			const token = getToken();
			uni.request({
				url: BASE_URL + `/api/GetClientScreenshot?clientId=${clientId}`,
				method: "GET",
				responseType: "arraybuffer",
				header: token ? { 'Authorization': 'Bearer ' + token } : {},
				success: (res) => {
					if (res.statusCode === 200) {
						const base64 = uni.arrayBufferToBase64(res.data);
						resolve(base64);
					} else if (res.statusCode === 401) {
						处理未授权();
						reject(res);
					} else {
						reject(res);
					}
				},
				fail: (err) => {
					reject(err);
				},
			});
		});
	},
	deleteClientScreenshot: (clientId) => request({
		url: `/api/DeleteClientScreenshot?clientId=${clientId}`,
		method: "DELETE"
	}),

	// 任务状态相关
	getTaskStatuses: (userId) => {
		if (!userId) {
			return Promise.reject(new Error('UserId is required'));
		}
		return request({
			url: `/api/GetTaskStatuses?userId=${userId}`
		});
	},
	createTaskStatus: (taskStatus) => request({
		url: "/api/CreateTaskStatus",
		method: "POST",
		data: taskStatus
	}),
	deleteTaskStatusesByClientId: (clientId) => request({
		url: `/api/DeleteTaskStatusesByClientId?clientId=${clientId}`,
		method: "DELETE"
	}),

	// 头像相关
	getHeadPic: async (clientId, name) => {
		return new Promise((resolve, reject) => {
			const token = getToken();
			uni.downloadFile({
				url: BASE_URL +
					`/api/GetHeadPic?clientId=${clientId}&name=${encodeURIComponent(name || "")}`,
				header: token ? { 'Authorization': 'Bearer ' + token } : {},
				success: (res) => {
					if (res.statusCode === 200) {
						resolve(res.tempFilePath);
					} else {
						reject(res);
					}
				},
				fail: (err) => {
					reject(err);
				},
			});
		});
	},
	getTaskStatusHeadPics: (userId) => {
		if (!userId) {
			return Promise.reject(new Error('UserId is required'));
		}
		return request({
			url: `/api/GetTaskStatusHeadPics?userId=${userId}`
		});
	},
	createTaskStatusHeadPic: (formData) => request({
		url: "/api/CreateTaskStatusHeadPic",
		method: "POST",
		data: formData
	}),
	getTaskStatusHeadPicByTaskStatusId: (taskStatusId) => {
		return new Promise((resolve, reject) => {
			const token = getToken();
			uni.downloadFile({
				url: BASE_URL +
					`/api/GetTaskStatusHeadPicByTaskStatusId?taskStatusId=${taskStatusId}`,
				header: token ? { 'Authorization': 'Bearer ' + token } : {},
				success: (res) => {
					if (res.statusCode === 200) {
						resolve(res.tempFilePath);
					} else {
						reject(res);
					}
				},
				fail: (err) => {
					reject(err);
				},
			});
		});
	},
	deleteTaskStatusHeadPic: (taskStatusId) => request({
		url: `/api/DeleteTaskStatusHeadPic?taskStatusId=${taskStatusId}`,
		method: "DELETE"
	}),

	// 广告相关
	getAdvertisements: () => request({
		url: "/api/advertisements"
	}),
	createAdvertisement: (ad) => request({
		url: "/api/advertisements",
		method: "POST",
		data: ad
	}),

	// 命令转发
	sendCommand: (clientId, command) => request({
		url: "/api/SendCommand",
		method: "POST",
		data: {
			ClientId: clientId,
			Command: command
		}
	}),

	// 任务队列更新
	updateTaskQueue: (clientId, taskQueueJson) => request({
		url: "/api/UpdateTaskQueue",
		method: "POST",
		data: {
			ClientId: clientId,
			TaskQueueJson: taskQueueJson
		}
	}),

	// 系统配置相关
	getRandomUrl: () => request({
		url: "/getUrl"
	}),
	getEncryptedSystemFingerprint: (text) => request({
		url: `/getEncrypted?text=${encodeURIComponent(text)}`
	}),
	getDecryptedNumber: (text) => request({
		url: `/getDecrypted?text=${encodeURIComponent(text)}`
	}),
	getVersionInfo: (name) => request({
		url: `/getVersionInfo?text=${encodeURIComponent(name)}`
	}),

	getBaseUrl: () => BASE_URL
};

export default api;